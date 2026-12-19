
using System;
using System.Collections.Generic;
class PalaceTaskRuntime{public bool Completed; public string TaskId; }
class Row{public PalaceTaskRuntime Runtime;}
struct Vector2{public float x,y;public Vector2(float a,float b){x=a;y=b;}}
struct Vector3{
 public float x,y,z;public static Vector3 up=>new(){y=1};public static Vector3 forward=>new(){z=1};
 public static Vector3 operator +(Vector3 a,Vector3 b)=>new(){x=a.x+b.x,y=a.y+b.y,z=a.z+b.z};
 public static Vector3 operator -(Vector3 a,Vector3 b)=>a+b*(-1);
 public static Vector3 operator *(Vector3 a,float f)=>new(){x=a.x*f,y=a.y*f,z=a.z*f};
}
enum Space{World}
struct Quaternion{
 float pitch,yaw;public static Quaternion Euler(float p,float y,float z)=>new(){pitch=p*MathF.PI/180,yaw=y*MathF.PI/180};
 public static Vector3 operator *(Quaternion q,Vector3 v)=>new(){x=MathF.Sin(q.yaw)*MathF.Cos(q.pitch),z=MathF.Cos(q.yaw)*MathF.Cos(q.pitch),y=-MathF.Sin(q.pitch)};
}
class Gait{public float Lean=>0;}
class Transform{public Vector3 position,eulerAngles;public void Rotate(Vector3 v,float a,Space s){eulerAngles.y+=a;}}
static class Mathf{
 public static float Clamp01(float f)=>Math.Clamp(f,0,1);public static float Clamp(float f,float a,float b)=>Math.Clamp(f,a,b);
 public static float Abs(float f)=>Math.Abs(f);public static float Sign(float f)=>Math.Sign(f);
 public static float Lerp(float a,float b,float t)=>a+(b-a)*t;public static float Exp(float x)=>MathF.Exp(x);
 public static float SmoothStep(float a,float b,float t)=>a+(b-a)*t*t*(3-2*t);
 public static float InverseLerp(float a,float b,float x)=>Clamp01((x-a)/(b-a));
}
class Map{public class MapRules{public static MapRules Current=new();public bool Palace=true;}}
class Intent{public bool SwitchHand;public float Scroll;}
class Probe{
 List<Row> rows=new();
 public Transform transform=new();public bool Controlled=true,IsSquatting,IsCrouching,Immobile,GaitFalling,IsResting,IsCrawling;
 public float Sensitivity=.1f,Pitch,PitchLimit=75,RestLookYaw;
 public Probe posture=>this;public Probe movement=>this;public bool hand;
 public void ToggleActiveHand(){hand=!hand;}
 T GetComponent<T>()where T:class=>null;
private PalaceTaskRuntime selected;
        public bool Locating { get; private set; }
        public string SelectedId => selected?.TaskId;

        public void SelectRow(int index)
        {
            var next = index >= 0 && index < rows.Count ? rows[index].Runtime : null;
            selected = next == selected || next == null || next.Completed ? null : next;
            Locating = false;
        }

        public void ToggleLocation()
        {
            Locating = selected != null && !selected.Completed && !Locating;
        }
        public float PalaceZoom { get; private set; }
        public void AdjustPalaceZoom(float steps) => PalaceZoom = Mathf.Clamp01(PalaceZoom - steps * .125f);

        public void Look(Vector2 delta)
        {
            if (!Controlled || (posture.IsSquatting && !IsCrouching) || Immobile || GaitFalling) return;
            if (posture.IsResting) RestLookYaw = Mathf.Clamp(RestLookYaw + delta.x * Sensitivity,-80,80);
            else { RestLookYaw = 0; transform.Rotate(Vector3.up, delta.x * Sensitivity, Space.World); }
            Pitch = Mathf.Clamp(Pitch - delta.y * Sensitivity, -PitchLimit, PitchLimit);
        }
        
 void EndFrame(){if (selected != null && selected.Completed) SelectRow(-1);
            }
 void Input(float scroll,bool tab=false,bool choosing=false){var intent=new Intent{Scroll=scroll,SwitchHand=tab};var owner=this;bool wheel = Mathf.Abs(intent.Scroll) > .01f && !choosing;
                    if (intent.SwitchHand || (wheel && !Map.MapRules.Current.Palace)) owner.ToggleActiveHand();
                    if (wheel && Map.MapRules.Current.Palace && !owner.posture.IsResting && !owner.movement.IsCrawling)
                        owner.AdjustPalaceZoom(Mathf.Sign(intent.Scroll));
                }
 Vector3 Camera(){
  var Target=this;var localInput=this;float crouch=0;
  bool manual = Map.MapRules.Current.Palace;
                float requested = manual ? localInput.PalaceZoom :
                    Mathf.SmoothStep(0, 1, Mathf.InverseLerp(40, 70, Target.Pitch));
                float overview=requested;float pitch = Target.Pitch <= 35 ? Target.Pitch : 35 + 30 * (1 - Mathf.Exp(-(Target.Pitch - 35) / 30));
                // Palace pullback follows body yaw only. Mouse pitch cannot translate the rig.
                if (manual) pitch = Mathf.Lerp(Target.Pitch, 57f, overview);
                var rotation = Quaternion.Euler(pitch, Target.transform.eulerAngles.y, -(Target.GetComponent<Gait>()?.Lean ?? 0) * 4);
                var center = Target.transform.position + Vector3.up * Mathf.Lerp(.72f, .48f, crouch);
                var orbit = manual ? Quaternion.Euler(57f, Target.transform.eulerAngles.y, 0) : rotation;
                var overviewPosition = center - orbit * Vector3.forward * Mathf.Lerp(2.8f, 2.3f, crouch);
                
  return overviewPosition*overview;
 }
 static void Check(bool v){if(!v)throw new Exception("failed");}
 static void Main(){
 var a=new Probe();var b=new Probe();
 for(int i=0;i<5;i++)a.rows.Add(new Row{Runtime=new PalaceTaskRuntime{TaskId="Task"+i}});
 a.ToggleLocation();Check(!a.Locating&&a.SelectedId==null);
 for(int i=0;i<5;i++){
 a.SelectRow(i); Check(!a.Locating&&a.SelectedId=="Task"+i);
 a.ToggleLocation();Check(a.Locating&&!b.Locating);a.ToggleLocation();Check(!a.Locating);
 a.ToggleLocation();a.SelectRow(i);Check(!a.Locating&&a.SelectedId==null);
 a.SelectRow(i);a.ToggleLocation();a.SelectRow((i+1)%5);Check(!a.Locating);
 a.SelectRow(-1);Check(a.SelectedId==null);
 }
 a.SelectRow(2);a.ToggleLocation();a.rows[2].Runtime.Completed=true;a.EndFrame();Check(!a.Locating&&a.SelectedId==null);
 a.Look(new(350,0));Check(a.transform.eulerAngles.y==35);
 for(int i=0;i<10;i++){var start=a.Camera();a.Look(new(0,2000));var end=a.Camera();Check(a.Pitch==-75&&start.Equals(end));a.Look(new(0,-2000));Check(a.Pitch==75&&start.Equals(a.Camera()));a.Input(-120);}
 Check(a.PalaceZoom==1&&!a.hand&&b.PalaceZoom==0);
 a.Input(120,false,true);Check(a.PalaceZoom==1);
 a.Input(0,true);Check(a.hand);
 for(int i=0;i<11;i++)a.Input(120);Check(a.PalaceZoom==0&&a.hand);
 Map.MapRules.Current.Palace=false;a.Input(-120);Check(!a.hand&&a.PalaceZoom==0);
 Console.WriteLine("PASS selection x5, cancel, reselect, completion, local isolation, yaw, pitch/zoom separation, zoom limits, Tab, choice priority, other map wheel");
 }
}
