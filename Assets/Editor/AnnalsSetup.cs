using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using NatureCalls.Archive;
using NatureCalls.Facility;
using NatureCalls.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace NatureCalls.Editor
{
    public static class AnnalsSetup
    {
        // Bake authored prompts, tool use and timing without loading a gameplay scene in the lobby.
        static void PrintTasks(Transform[] nodes)
        {
            var catalog=AssetDatabase.LoadAssetAtPath<PalaceTaskCatalog>("Assets/Settings/PalaceTasks/PalaceTaskCatalog.asset");
            var stations=nodes.Select(t=>t.GetComponent<PalaceTaskStation>()).Where(s=>s).ToArray();
            var tools=nodes.Select(t=>t.GetComponent<PalaceTaskTool>()).Where(s=>s).ToArray();
            var objects=nodes.Select(t=>t.GetComponent<PalaceTaskObject>()).Where(s=>s).ToArray();
            var moves=nodes.Select(t=>t.GetComponent<PalaceTaskMovable>()).Where(s=>s).ToArray();
            var lines=new List<string>();
            var uses=new Dictionary<string,List<string>>();
            string N(float value)=>value.ToString("0.##",CultureInfo.InvariantCulture);
            foreach(var task in catalog.Definitions)
            {
                string id=task.TaskId, room=stations.First(s=>s.TaskId==id).Room;
                var steps=new List<string>();
                foreach(var step in task.Steps)
                {
                    if(step.Kind==TaskStepKind.Wait){steps.Add("等待 "+N(step.WaitSeconds)+" 秒");continue;}
                    if(step.Kind==TaskStepKind.Move)
                    {
                        var item=moves.First(m=>m.ObjectId==step.ObjectId);
                        steps.Add($"摆放{item.DisplayName}（{N(item.PositionTolerance)} m / {N(item.RotationTolerance)}°）");
                        continue;
                    }
                    var obj=objects.First(o=>o.ObjectId==step.ObjectId);
                    var action=obj.Rules.First(r=>r.RuleId==step.RuleId);
                    var tool=tools.FirstOrDefault(t=>t.ToolId==step.ToolId && t.OwnerTaskIds.Contains(id));
                    string suffix=action.ConsumeTool?"〔装〕":action.ReleaseHeld?"〔放〕":"";
                    string line=(tool?tool.DisplayName:"空手")+" · "+action.Prompt+suffix;
                    if(steps.Count>0 && (steps.Last()==line || steps.Last().StartsWith(line+"×")))
                    {
                        int repeat=steps.Last()==line?1:int.Parse(steps.Last().Substring(line.Length+1));
                        steps[steps.Count-1]=line+"×"+(repeat+1);
                    }
                    else steps.Add(line);
                    if(!tool)continue;
                    if(!uses.TryGetValue(tool.ToolId,out var jobs))uses.Add(tool.ToolId,jobs=new List<string>());
                    string job=$"{id} {room} · {obj.DisplayName} · {action.Prompt} {N(obj.HoldDuration)} 秒{suffix}";
                    if(!jobs.Contains(job))jobs.Add(job);
                }
                lines.Add($"{id}|{task.TaskName}|{room}|"+string.Join(" → ",steps));
            }
            foreach(var pair in uses.OrderBy(p=>p.Key,System.StringComparer.Ordinal))
                lines.Add($"tool.{pair.Key}|{tools.First(t=>t.ToolId==pair.Key).DisplayName}|工具|"+string.Join("。",pair.Value));
            string path="Assets/Resources/Annals.txt";
            File.WriteAllText(path,string.Join("\n",lines)+"\n",new System.Text.UTF8Encoding(false));
            AssetDatabase.ImportAsset(path);
        }

        [MenuItem("NatureCalls/Rebuild Annals models")]
        public static void Build()
        {
            const string path="Assets/Resources/AnnalsModels.asset";
            var lib=AssetDatabase.LoadAssetAtPath<ArchiveModels>(path);
            if(!lib){lib=ScriptableObject.CreateInstance<ArchiveModels>();AssetDatabase.CreateAsset(lib,path);}
            lib.parts.Clear();
            void Capture(string key, Transform root)
            {
                if(!root || lib.parts.Any(p=>p.id==key)) return;
                foreach(var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(!mf.sharedMesh || !mf.TryGetComponent<MeshRenderer>(out var r) || !r.enabled) continue;
                    var t=mf.transform;
                    var inv=Quaternion.Inverse(root.rotation);
                    lib.parts.Add(new ArchiveModels.Part{id=key,name=mf.name,mesh=mf.sharedMesh,materials=r.sharedMaterials,
                        position=inv*(t.position-root.position),rotation=inv*t.rotation,scale=t.lossyScale});
                    if(key=="rack" || key=="roll") Debug.Log($"Annals {key} {mf.name} {r.bounds.ToString("F3")}");
                }
            }
            foreach(var mesh in Resources.Load<GameObject>("PalaceItems/PalaceItems").GetComponentsInChildren<MeshFilter>(true))
                Capture(mesh.name,mesh.transform);
            foreach(var key in new[]{"rack","roll"})
                Capture(key,AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/Supplies/Supplies-PaperRoll"+(key=="rack"?"Holder":"")+".fbx").transform);
            foreach(string map in new[]{"Palace","Prison","SpaceMapV2Prototype"})
            {
                var scene=EditorSceneManager.OpenPreviewScene("Assets/Scenes/"+map+".unity");
                try
                {
                    var nodes=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
                    if (map=="Palace") PrintTasks(nodes);
                    foreach(var t in nodes)
                    {
                        if(t.TryGetComponent<Item>(out var item))
                            Capture(item is PalaceTaskTool tool ? ArchiveCatalog.Tool(tool.ToolId) :
                                item.name=="Steel plate"?"plate":item.name=="Hammer"?"hammer":item.GetType().Name,t);
                        if(t.TryGetComponent<Map.SpaceOxygenStation>(out _)) Capture("oxygen",t);
                        if(t.TryGetComponent<Map.SpaceHandrail>(out _)) Capture("rail",t);
                        if(t.TryGetComponent<Map.CabinDoorTransit>(out _)) Capture("door",t);
                        if(t.name=="Emergency shelter") Capture("shelter",t);
                        if(t.name.StartsWith("Capsule_HollowShell")) Capture("capsule",t.parent);
                        if(t.TryGetComponent<Toilet>(out _)) Capture("pit",t);
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            Capture("rail",AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/SpaceMapV2/Models/Handrail.fbx").transform);
            Capture("door",AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/SpaceMapV2/Models/CabinDoor.fbx").transform);
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            Debug.Log("Annals meshes: "+string.Join(", ",lib.parts.Select(x=>x.id).Distinct()));
        }
    }
}
