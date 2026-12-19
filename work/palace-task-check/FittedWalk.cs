using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using UnityEngine;
using NatureCalls.Tasks;
using NatureCalls.Facility;
namespace UnityEngine {
 public class MinAttribute:Attribute{public MinAttribute(float f){}}
 public class GameObject{public bool activeSelf; public void SetActive(bool a)=>activeSelf=a;}
 public static class Time{public static float deltaTime=>.02f;}
 public static class Mathf{public static float Abs(float x)=>Math.Abs(x);public static float Clamp(float x,float a,float b)=>Math.Clamp(x,a,b);public static float Min(float a,float b)=>Math.Min(a,b);}
 public record struct Vector3(float x,float y,float z){
 public static Vector3 up=>new(0,1,0);public static Vector3 forward=>new(0,0,1);
 public static float Distance(Vector3 a,Vector3 b)=>MathF.Sqrt((a.x-b.x)*(a.x-b.x)+(a.y-b.y)*(a.y-b.y)+(a.z-b.z)*(a.z-b.z));
 public static Vector3 operator +(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
 public static Vector3 operator *(Vector3 a,float s)=>new(a.x*s,a.y*s,a.z*s);
 public static Vector3 operator -(Vector3 a,Vector3 b)=>new(a.x-b.x,a.y-b.y,a.z-b.z);
 public Vector3 normalized=>this;public static Vector3 ProjectOnPlane(Vector3 a,Vector3 b)=>a;
 public static float SignedAngle(Vector3 a,Vector3 b,Vector3 up)=>MathF.Atan2(b.x,b.z)*57.29578f-MathF.Atan2(a.x,a.z)*57.29578f;
 }
 public class Transform{public Vector3 position,forward=Vector3.forward,right=new(1,0,0);}
 public class Collider{public Vector3 ClosestPoint(Vector3 p)=>p;}
 public struct Quaternion{public static Vector3 operator *(Quaternion a,Vector3 v)=>v;}
}
namespace NatureCalls.Facility {
 public class Player {public Transform transform=new();public int ActiveHand;public Vector3 ViewOrigin=>transform.position+new Vector3(0,1.4f,0);public Item[] slots=new Item[2];}
 public class Item{public Transform transform=new();public Player PickedUpBy;public static Item FindInSlot(Player p,int i)=>p.slots[i];public void Release(){var p=PickedUpBy;p.slots[p.ActiveHand]=null;PickedUpBy=null;}}
 public class InteractionContext{public Player Player=new(); public bool Busy;}
 public interface IHoldInteractable{}
 public abstract class InteractableComponent{public Transform transform=new();public T GetComponent<T>() where T:class=>null;protected virtual void OnEnable(){} public abstract string Prompt(InteractionContext c);public abstract bool CanInteract(InteractionContext c);public abstract bool Perform(InteractionContext c);}
}
namespace NatureCalls.Tasks{
 public class PalaceTaskTool:Item{public string[] OwnerTaskIds;public string ToolId,DisplayName;public bool Installed;public bool OwnedBy(string t)=>OwnerTaskIds.Contains(t); public void InstallInto(Transform t){Installed=true;Release();}public void ReleaseTo(Vector3 v){transform.position=v;Release();}}
 public class PalaceTaskMovable:Item{public string ObjectId,DisplayName;public Quaternion TargetRotation;public Vector3 TargetPosition;public float PlacementDistance,FloorY;public float RotationTolerance,PositionTolerance;
 public bool TryReadTaskField(string f,out float v){float d=Vector3.Distance(transform.position,TargetPosition);v=f=="Distance"?d:f=="InPlace"?(d<=PositionTolerance?1:0):f=="FoldLevel"&&d>PositionTolerance?60:0;return true;}}
 public class PalaceTaskManager{
 public static PalaceTaskManager Current;public TaskDefinitionData task;public Dictionary<string,object> map=new();
 public object GetObject(string k)=>map[k];public TaskDefinitionData GetDefinition(string k)=>task;
 public bool TryRead(string k,string f,out float v)=>map[k] is PalaceTaskObject o?o.TryReadTaskField(f,out v):((PalaceTaskMovable)map[k]).TryReadTaskField(f,out v);
 public bool Done()=>task.Conditions.All(c=>TryRead(c.ObjectId,c.Field,out float x)&&TaskCompareOps.Test(x,c.Compare,c.Value));
 public void OnWorldChanged(){}
 }
}
class Run {
 static JsonSerializerOptions opt=new(){IncludeFields=true};
 static Vector3 V(JsonElement e,string key){var a=e.GetProperty(key).Deserialize<float[]>();return new(a[0],a[1],a[2]);}
 static void Main(){
 var data=JsonDocument.Parse(System.IO.File.ReadAllText("work/palace-task-check/fitted-scene.json")).RootElement;
 foreach(var d in data[0].Deserialize<TaskDefinitionData[]>(opt)){
 var mgr=PalaceTaskManager.Current=new(){task=d};var tools=new List<PalaceTaskTool>();var c=new InteractionContext();var p=c.Player;
 foreach(var e in data[1].EnumerateArray()){
 if(e.GetProperty("OwnerTaskIds")[0].GetString()!=d.TaskId)continue;
 var pos=V(e,"pos");
 if(e.TryGetProperty("ToolId",out _)){var t=e.Deserialize<PalaceTaskTool>(opt);t.transform.position=pos;tools.Add(t);}
 else if(e.TryGetProperty("dest",out _)){var m=e.Deserialize<PalaceTaskMovable>(opt);m.transform.position=pos;m.TargetPosition=V(e,"dest");mgr.map[m.ObjectId]=m;}
 else{var f=e.Deserialize<PalaceTaskObject>(opt);f.transform.position=pos;f.ResetTaskState();mgr.map[f.ObjectId]=f;}
 }
 var trace=new List<string>();var arr=tools.ToArray();
 if(Environment.GetEnvironmentVariable("PALACE_CHECK")=="busy"){
  p.slots[0]=new Item{PickedUpBy=p};p.slots[1]=new Item{PickedUpBy=p};
  Array.Reverse(arr);
 }
 try{
 for(int i=0;i<65&&!mgr.Done();i++){
 var a=p.slots[p.ActiveHand];var b=p.slots[1-p.ActiveHand];
 if(!PalaceTaskHint.Resolve(mgr,d,arr,a,b,out var pt,out var hint))throw new Exception("no hint");
 trace.Add(hint);
 if(hint.Contains("WASD")){p.transform.position=pt;p.transform.forward=new(1,0,0);continue;}
 if(hint.Contains("转 ")&&hint.Contains("对齐")){p.transform.forward=Vector3.forward;continue;}
 if(!hint.Contains("按 F"))p.transform.position=new(pt.x,pt.y<1.8f?0:1.8f,pt.z-.65f);
 if(hint.Contains("Tab")){p.ActiveHand=1-p.ActiveHand;continue;}
 if(hint.StartsWith("移开")){a.transform.position=p.transform.position+new Vector3(.5f,.1f,0);a.Release();continue;}
 if(hint.StartsWith("短按")){
 var tool=arr.Cast<Item>().Concat(mgr.map.Values.OfType<PalaceTaskMovable>()).First(t=>t.transform.position==pt&&t.PickedUpBy==null&&!(t is PalaceTaskTool tt&&tt.Installed));
 if(a!=null)p.ActiveHand=1-p.ActiveHand;
 p.slots[p.ActiveHand]=tool;tool.PickedUpBy=p;continue;}
 if(hint.Contains("按 F")){var prop=(PalaceTaskMovable)a;var release=p.transform.position+p.transform.forward*prop.PlacementDistance;release.y=prop.FloorY+(prop.TargetPosition.y-prop.FloorY)+.006f;a.transform.position=release;a.Release();continue;}
 if(hint.StartsWith("等待")){foreach(var o in mgr.map.Values.OfType<PalaceTaskObject>())o.AdvanceAuto(Environment.GetEnvironmentVariable("PALACE_CHECK")=="busy"?30:3);continue;}
 var f=mgr.map.Values.OfType<PalaceTaskObject>().Single(o=>o.transform.position==pt);
 if(!hint.EndsWith(f.Prompt(c).Split("  ").Last())||!f.Perform(c))throw new Exception("interaction: "+f.Prompt(c));
 }
 if(!mgr.Done())throw new Exception("loop");
 Console.WriteLine(d.TaskId+" OK "+trace.Count+" "+string.Join(" → ",trace));
 }catch(Exception ex){Console.WriteLine(d.TaskId+" FAIL "+ex.Message+" "+string.Join("/",trace.TakeLast(4)));}
 }
 }
}
